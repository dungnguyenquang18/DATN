function makeInputSelect(selector, options, config = {}) {
    const $input = $(selector);

    const {
        valueField = 'value',
        textField = 'text',
        create = false
    } = config;

    // Bọc input
    const $wrapper = $('<div class="input-select-wrapper"></div>');
    $input.wrap($wrapper);

    const $dropdown = $('<div class="input-select-dropdown"></div>');
    $input.after($dropdown);

    let selectedIndex = -1;

    function render(keyword = '') {
        keyword = keyword.toLowerCase();

        const filtered = options.filter(item => {
            const text = String(item[textField] ?? '');
            return text.toLowerCase().includes(keyword);
        });

        $dropdown.empty();

        filtered.forEach((item, index) => {
            const value = item[valueField];
            const text = item[textField];

            $('<div class="input-select-option"></div>')
                .text(text)
                .attr('data-value', value)
                .data('item', item)
                .on('mousedown', function () {
                    $input.val(value);
                    $dropdown.hide();
                    selectedIndex = -1;

                    $input.trigger('input').trigger('change');
                })
                .appendTo($dropdown);
        });

        if (create && keyword && filtered.length === 0) {
            $('<div class="input-select-create"></div>')
                .text(`Tạo "${$input.val()}"`)
                .on('mousedown', function () {
                    $dropdown.hide();
                    selectedIndex = -1;
                    $input.trigger('input').trigger('change');
                })
                .appendTo($dropdown);
        }

        selectedIndex = -1;

        if ($dropdown.children().length) {
            $dropdown.show();
        } else {
            $dropdown.hide();
        }
    }

    $input.on('focus', function () {
        render($(this).val());
    });

    $input.on('input', function () {
        render($(this).val());
    });

    $input.on('keydown', function (e) {
        const $items = $dropdown.children();

        if (!$items.length) return;

        if (e.key === 'ArrowDown') {
            e.preventDefault();

            selectedIndex++;

            if (selectedIndex >= $items.length) {
                selectedIndex = 0;
            }

            $items.removeClass('active');
            $items.eq(selectedIndex).addClass('active');

            return;
        }

        if (e.key === 'ArrowUp') {
            e.preventDefault();

            selectedIndex--;

            if (selectedIndex < 0) {
                selectedIndex = $items.length - 1;
            }

            $items.removeClass('active');
            $items.eq(selectedIndex).addClass('active');

            return;
        }

        if (e.key === 'Enter') {
            if (selectedIndex >= 0) {
                e.preventDefault();

                $items.eq(selectedIndex).trigger('mousedown');
            }

            return;
        }

        if (e.key === 'Escape') {
            $dropdown.hide();
            selectedIndex = -1;
        }
    });

    // Click ra ngoài thì đóng
    $(document).on('mousedown', function (e) {
        if (!$(e.target).closest($wrapper).length) {
            $dropdown.hide();
            selectedIndex = -1;
        }
    });

    return {
        refresh() {
            render($input.val());
        },

        setOptions(newOptions) {
            options = newOptions;
            render($input.val());
        },

        destroy() {
            $dropdown.remove();
            $input.unwrap();
        }
    };
}